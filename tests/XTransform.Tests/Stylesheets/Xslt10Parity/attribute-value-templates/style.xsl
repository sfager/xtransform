<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="/"><list><xsl:for-each select="library/book"><item id="{@id}" label="{title} ({@year})" braces="{{literal}}" n="{position()}-{last()}" t="{tags/tag}"/></xsl:for-each></list></xsl:template>
</xsl:stylesheet>
