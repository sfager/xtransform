<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:attribute-set name="common"><xsl:attribute name="class">c1</xsl:attribute><xsl:attribute name="data-x">1</xsl:attribute></xsl:attribute-set>
<xsl:attribute-set name="more" use-attribute-sets="common"><xsl:attribute name="class">c2</xsl:attribute></xsl:attribute-set>
<xsl:template match="/"><out xsl:use-attribute-sets="common"><xsl:for-each select="library/book[position() &lt; 3]"><xsl:element name="{concat('b-', @id)}" use-attribute-sets="more"><xsl:attribute name="lang"><xsl:value-of select="@lang"/></xsl:attribute><xsl:attribute name="lang">override</xsl:attribute><xsl:value-of select="title"/></xsl:element></xsl:for-each></out></xsl:template>
</xsl:stylesheet>
